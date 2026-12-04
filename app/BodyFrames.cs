using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace CapriDesktop
{
#if CHECKS
    internal sealed partial class Companion
    {

        // Her art and a worn skin (CAPRI_SKIN_CHECK) drawn the way she is: every loop at its first and middle frame, and her
        // standing, perch and lying loops talking, facing left, on her CPU and tweened, a sheet a look in the run's folder.
        private void SmokeSkinLayers(List<string> checks, string output)
        {
            string skinWas = SkinFolder, speechWas = speech;
            bool refusedWas = cardRefused, facingWas = facingLeft;
            int mixWas = perchMix;
            Clip clipWas = clip, blinkWas = blinkWith;
            string asked = Environment.GetEnvironmentVariable("CAPRI_SKIN_CHECK"), under = Environment.GetEnvironmentVariable("CAPRI_SKIN_UNDER");
            string[] layersWas = SkinAccessories;
            List<string> looks = new List<string> { null };
            if (!string.IsNullOrEmpty(asked) && Directory.Exists(asked)) looks.Add(asked);
            // The worn skin stacked over another, as her stack draws it: the one under whole, this one's changes on top.
            if (looks.Count > 1 && !string.IsNullOrEmpty(under) && Directory.Exists(under)) looks.Add(under + "|" + asked);
            string[] loops = { "idle", "walk", "grin", "glitch", "dangle", "sleep", "wake", "arrive", "leave", "blink", "blinkGlitch", "perch", "perchGlitch", "perchDance", "perchArrive", "perchLeave", "perchBlink", "laydown", "laydownSleep", "laydownGlitch", "laydownLeave", "laydownBlink" };
            try
            {
                foreach (string look in looks)
                {
                    string[] parts = look == null ? new string[] { null } : look.Split('|');
                    SkinFolder = parts[0];
                    SkinAccessories = parts.Length > 1 ? new[] { "~" + parts[1] } : new string[0];
                    Reskinned();
                    List<KeyValuePair<string, Bitmap[]>> rows = new List<KeyValuePair<string, Bitmap[]>>();
                    Action<string, Clip, bool, bool, bool, int> take = delegate(string name, Clip loop, bool talking, bool left, bool onCard, int mix)
                    {
                        // Each cell drawn straight, as SmokeBodyPerch does, so a loop shows even where she isn't seated for it.
                        Bitmap[] pair = new Bitmap[2];
                        for (int k = 0; k < 2; k++)
                        {
                            facingLeft = left;
                            cardRefused = !onCard;
                            perchMix = 0;
                            drawnClip = null;
                            RenderFrame();
                            perchMix = mix;
                            clip = loop;
                            int cell = k == 0 ? 0 : loop.Count / 2;
                            Clip shown = loop;
                            // Talking as RenderFrame has it: her talking frames sat or lying, a mouth only standing (MouthCell).
                            int talk = -1;
                            if (talking && loop == perch) { perchTalk.Load(left); shown = perchTalk; }
                            else if (talking && loop == laydown) { laydownTalk.Load(left); shown = laydownTalk; }
                            else if (talking) talk = 1;
                            if (left) shown.Load(true);
                            double now = clock.Elapsed.TotalSeconds;
                            bodySurface.ClearBody();
                            Dictionary<string, int> drewWas = new Dictionary<string, int>(drewBy);
                            Bitmap tween = mix > 0 ? Tween(shown, cell, (cell + 1) % shown.Count) : null;
                            if (!CopyBody(bodySurface, shown, cell, talk, tween, now))
                                using (Graphics graphics = Graphics.FromImage(frame)) Draw(graphics, shown, cell, talk, tween, true, now);
                            pair[k] = new Bitmap(frame);
                            if (k == 0)
                                foreach (KeyValuePair<string, int> way in drewBy)
                                {
                                    int had;
                                    if (!drewWas.TryGetValue(way.Key, out had) || had != way.Value) name += "\n" + way.Key;
                                }
                        }
                        rows.Add(new KeyValuePair<string, Bitmap[]>(name, pair));
                    };
                    foreach (string named in loops)
                    {
                        System.Reflection.FieldInfo field = typeof(Companion).GetField(named, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        Clip loop = field == null ? null : field.GetValue(this) as Clip;
                        if (loop == null || loop.Count == 0) continue;
                        take(named, loop, false, false, true, 0);
                    }
                    foreach (Clip loop in new[] { idle, perch, laydown })
                    {
                        string named = loop == idle ? "idle" : loop == perch ? "perch" : "laydown";
                        take(named + " talking", loop, true, false, true, 0);
                        take(named + " talking left", loop, true, true, true, 0);
                        take(named + " left", loop, false, true, true, 0);
                        take(named + " cpu", loop, false, false, false, 0);
                        take(named + " talking cpu", loop, true, false, false, 0);
                        if (loop != idle) take(named + " tween", loop, false, false, true, 128);
                    }
                    int wide = rows[0].Value[0].Width / 2, tall = rows[0].Value[0].Height / 2, label = 150;
                    using (Bitmap sheet = new Bitmap(label + wide * 2, tall * rows.Count))
                    using (Graphics paint = Graphics.FromImage(sheet))
                    using (Font words = new Font("Segoe UI", 9f))
                    {
                        paint.Clear(Color.FromArgb(255, 40, 40, 44));
                        for (int r = 0; r < rows.Count; r++)
                        {
                            paint.DrawString(rows[r].Key, words, Brushes.White, 4, r * tall + 4);
                            for (int k = 0; k < 2; k++) paint.DrawImage(rows[r].Value[k], new Rectangle(label + k * wide, r * tall, wide, tall));
                            foreach (Bitmap drawn in rows[r].Value) drawn.Dispose();
                        }
                        sheet.Save(Path.Combine(output, "skin-layers-" + (look == null ? "hers" : string.Join("+", Array.ConvertAll(parts, part => Path.GetFileName(part.TrimEnd(Path.DirectorySeparatorChar, '/'))))) + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                checks.Add("PASS her loops drawn in her art" + (looks.Count > 1 ? " and in the worn skin" : "") + " for a look (skin-layers-*.png)");
            }
            finally
            {
                SkinFolder = skinWas;
                SkinAccessories = layersWas;
                Reskinned();
                cardRefused = refusedWas;
                facingLeft = facingWas;
                perchMix = mixWas;
                speech = speechWas;
                blinkWith = blinkWas;
                Play(clipWas);
                drawnClip = null;
                RenderFrame();
            }
        }

        // A worn skin (CAPRI_SKIN_CHECK) in real frames, every pose, way, talk, tween and size: a frame unlike those either side
        // is saved with them and what drew it (skin-frames/).
        private void SmokeSkinFrames(List<string> checks, string output)
        {
            string asked = Environment.GetEnvironmentVariable("CAPRI_SKIN_CHECK");
            if (string.IsNullOrEmpty(asked) || !Directory.Exists(asked)) { checks.Add("SKIP a worn skin in real frames: CAPRI_SKIN_CHECK names no skin folder"); return; }
            string seconds = Environment.GetEnvironmentVariable("CAPRI_SKIN_SECONDS");
            double each = 4;
            if (!string.IsNullOrEmpty(seconds)) double.TryParse(seconds, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out each);
            string into = Path.Combine(output, "skin-frames");
            Directory.CreateDirectory(into);
            string skinWas = SkinFolder, speechWas = speech;
            string[] layersWas = SkinAccessories;
            bool refusedWas = cardRefused, facingWas = facingLeft, lyingWas = lying;
            int sizeWas = preferences.Size, fpsWas = preferences.PerchFps;
            Size canvasWas = Size;
            Ledge seatWas = seat;
            Point anchorWas = anchor;
            List<string> said = new List<string>();
            int frames = 0, cases = 0;
            try
            {
                SkinFolder = asked;
                SkinAccessories = new string[0];
                Reskinned();
                said.Add("skin " + asked + ", other layers " + SkinAccessories.Length + ", skins on in her mods " + ModList.SkinStack.Count);
                string line = "Okay so here is the thing about the weather today, it keeps going and going and going without a pause for breath at all";
                foreach (int size in new[] { MinSize, sizeWas, MaxSize })
                foreach (string pose in new[] { "idle", "walk", "perch", "lying" })
                foreach (bool left in new[] { false, true })
                foreach (bool talking in new[] { false, true })
                foreach (int fps in new[] { 30, 60 })
                {
                    if ((pose == "idle" || pose == "walk") && fps > 30) continue;
                    if (pose == "walk" && talking) continue;
                    if (preferences.Size != size) { preferences.Size = size; Size = CanvasSize(size); bodyCells.Clear(); }
                    preferences.PerchFps = fps;
                    cardRefused = false;
                    lying = false;
                    seat = pose == "perch" || pose == "lying" ? new Ledge { Floor = true, Left = anchor.X - 400, Right = anchor.X + Width + 400, Y = Hip().Y } : null;
                    facingLeft = left;
                    speech = null;
                    if (pose == "lying") { Play(perch); if (!LieDown()) { said.Add(size + " lying: she wouldn't lie down"); continue; } Play(laydown); }
                    else Play(pose == "perch" ? perch : pose == "walk" ? walk : idle);
                    if (talking) { speech = line; speechStart = clock.Elapsed.TotalSeconds; mouths = null; }
                    drawnClip = null;
                    string name = size + " " + pose + (left ? " left" : "") + (talking ? " talking" : "") + (fps > 30 ? " tween" : "");
                    cases++;
                    // The last three frames, what each drew, and the worst outliers so far.
                    Bitmap[] last = new Bitmap[3];
                    string[] drew = new string[3];
                    int[][] sigs = new int[3][];
                    List<KeyValuePair<double, string>> worst = new List<KeyValuePair<double, string>>();
                    List<Bitmap> sample = new List<Bitmap>();
                    double start = clock.Elapsed.TotalSeconds;
                    int taken = 0;
                    while (clock.Elapsed.TotalSeconds - start < each)
                    {
                        if (talking && speech == null) { speech = line; speechStart = clock.Elapsed.TotalSeconds; mouths = null; }
                        RenderFrame();
                        System.Threading.Thread.Sleep(8);
                        if (frame == null) continue;
                        int[] sig = Signature(frame);
                        if (sigs[2] != null && Apart(sig, sigs[2]) == 0) continue;
                        if (last[0] != null) last[0].Dispose();
                        last[0] = last[1]; last[1] = last[2]; last[2] = new Bitmap(frame);
                        sigs[0] = sigs[1]; sigs[1] = sigs[2]; sigs[2] = sig;
                        drew[0] = drew[1]; drew[1] = drew[2];
                        drew[2] = (drawnClip == null ? "none" : drawnClip.Title) + " cell " + drawnCell + (drawnClip != null && drawnClip.IsFlipped(drawnArt) ? " flipped" : "") + (drawnMix > 0 ? " mix " + drawnMix : "") + (drawnMouth >= 0 ? " mouth " + drawnMouth : "");
                        taken++;
                        frames++;
                        if (taken % 24 == 1 && sample.Count < 8) sample.Add(Half(frame));
                        if (sigs[0] == null) continue;
                        // How far the middle frame stands from both sides, past how far the sides stand from each other.
                        double odd = Math.Min(Apart(sigs[1], sigs[0]), Apart(sigs[1], sigs[2])) - Apart(sigs[0], sigs[2]);
                        if (odd <= 0.5) continue;
                        string what = odd.ToString("0.00") + ": " + drew[0] + " | " + drew[1] + " | " + drew[2];
                        worst.Add(new KeyValuePair<double, string>(odd, what));
                        worst.Sort((a, b) => b.Key.CompareTo(a.Key));
                        if (worst.Count > 3) worst.RemoveAt(3);
                        if (worst.IndexOf(new KeyValuePair<double, string>(odd, what)) >= 0)
                            SaveRow(Path.Combine(into, FrameName(name) + " odd " + odd.ToString("000.00") + ".png"), last);
                    }
                    said.Add(name + ": " + taken + " frames" + (worst.Count > 0 ? "; outliers " + string.Join("; ", worst.ConvertAll(one => one.Value).ToArray()) : ""));
                    SaveRow(Path.Combine(into, FrameName(name) + " sample.png"), sample.ToArray());
                    foreach (Bitmap one in sample) one.Dispose();
                    foreach (Bitmap one in last) if (one != null) one.Dispose();
                }
                File.WriteAllLines(Path.Combine(into, "frames.txt"), said.ToArray());
                checks.Add("PASS a worn skin in real frames: " + cases + " cases, " + frames + " frames, outliers listed in skin-frames/frames.txt");
            }
            finally
            {
                SkinFolder = skinWas;
                SkinAccessories = layersWas;
                Reskinned();
                preferences.Size = sizeWas;
                preferences.PerchFps = fpsWas;
                Size = canvasWas;
                bodyCells.Clear();
                cardRefused = refusedWas;
                facingLeft = facingWas;
                lying = lyingWas;
                seat = seatWas;
                anchor = anchorWas;
                Location = anchor;
                speech = speechWas;
                Play(seat != null ? perch : idle);
                drawnClip = null;
                RenderFrame();
            }
        }

        private static string FrameName(string name) { return name.Replace(' ', '_'); }

        // Every other pixel's colour and alpha, summed, for telling frames apart.
        private static unsafe int[] Signature(Bitmap image)
        {
            int wide = image.Width / 2, high = image.Height / 2;
            int[] sig = new int[wide * high];
            System.Drawing.Imaging.BitmapData data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                for (int y = 0; y < high; y++)
                {
                    uint* row = (uint*)((byte*)data.Scan0.ToPointer() + y * 2 * data.Stride);
                    for (int x = 0; x < wide; x++)
                    {
                        uint p = row[x * 2];
                        sig[y * wide + x] = (int)((p & 255) + ((p >> 8) & 255) + ((p >> 16) & 255) + (p >> 24));
                    }
                }
            }
            finally { image.UnlockBits(data); }
            return sig;
        }

        private static double Apart(int[] one, int[] two)
        {
            if (one.Length != two.Length) return 1000;
            long sum = 0;
            for (int i = 0; i < one.Length; i++) sum += Math.Abs(one[i] - two[i]);
            return (double)sum / one.Length;
        }

        private static Bitmap Half(Bitmap image)
        {
            Bitmap half = new Bitmap(Math.Max(1, image.Width / 2), Math.Max(1, image.Height / 2));
            using (Graphics paint = Graphics.FromImage(half)) paint.DrawImage(image, 0, 0, half.Width, half.Height);
            return half;
        }

        // Pictures side by side on her dark ground.
        private static void SaveRow(string file, Bitmap[] pictures)
        {
            int wide = 0, high = 1;
            foreach (Bitmap one in pictures) if (one != null) { wide += one.Width; high = Math.Max(high, one.Height); }
            if (wide == 0) return;
            using (Bitmap row = new Bitmap(wide, high))
            using (Graphics paint = Graphics.FromImage(row))
            {
                paint.Clear(Color.FromArgb(255, 40, 40, 44));
                int x = 0;
                foreach (Bitmap one in pictures) if (one != null) { paint.DrawImage(one, x, 0, one.Width, one.Height); x += one.Width; }
                row.Save(file, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        // Every perch frame, as tweened above 30 fps or not, on the card and on her CPU, in her own art and in a skin named by
        // CAPRI_SKIN_CHECK (an unzipped skin folder, for one a user wears): none may come out empty.
        private void SmokeBodyPerch(List<string> checks)
        {
            string skinWas = SkinFolder;
            bool refusedWas = cardRefused;
            int mixWas = perchMix, sizeWas = preferences.Size;
            Size canvasWas = Size;
            bool facingWas = facingLeft;
            Clip clipWas = clip;
            List<string> empty = new List<string>(), failed = new List<string>(), looks = new List<string> { null };
            string asked = Environment.GetEnvironmentVariable("CAPRI_SKIN_CHECK");
            if (!string.IsNullOrEmpty(asked) && Directory.Exists(asked)) looks.Add(asked);
            int drawn = 0, onCardCount = 0;
            OwnLook held = null;
            try
            {
                foreach (string look in looks)
                {
                    SkinFolder = look;
                    Reskinned();
                    // Every size in her menu, the ends and hers in every way, the rest on the card untweened.
                    List<int> sizes = new List<int>(OwnSizes);
                    if (!sizes.Contains(sizeWas)) sizes.Add(sizeWas);
                    foreach (int size in sizes)
                    foreach (bool left in new[] { false, true })
                    foreach (Clip loop in new[] { perch, laydown })
                    foreach (bool onCard in new[] { true, false })
                        foreach (int mix in new[] { 0, 128 })
                        {
                            bool full = size == MinSize || size == sizeWas || size == MaxSize;
                            if (!full && (!onCard || mix > 0)) continue;
                            if (preferences.Size != size) { preferences.Size = size; Size = CanvasSize(size); bodyCells.Clear(); }
                            facingLeft = left;
                            cardRefused = !onCard;
                            perchMix = mix;
                            clip = loop;
                            drawnClip = null;
                            RenderFrame();
                            clip = loop;
                            blinkWith = null;
                            double now = clock.Elapsed.TotalSeconds;
                            for (int cell = 0; cell < loop.Count; cell++)
                            {
                                bodySurface.ClearBody();
                                string where = (look == null ? "hers" : Path.GetFileName(look)) + " at " + size + (left ? " facing left" : "") + (loop == perch ? " perch" : " lying") + (onCard ? " card" : " cpu") + (mix > 0 ? " tween" : "") + " cell " + cell;
                                try
                                {
                                    Bitmap tween = mix > 0 ? Tween(loop, cell, (cell + 1) % loop.Count) : null;
                                    if (!CopyBody(bodySurface, loop, cell, -1, tween, now))
                                        using (Graphics graphics = Graphics.FromImage(frame)) Draw(graphics, loop, cell, -1, tween, true, now);
                                }
                                catch (Exception error) { failed.Add(where + ": " + error.Message + Where(error)); continue; }
                                drawn++;
                                // Reading her pose for a touch, as a pat does, leaves her canvas drawing into her window.
                                if (cell % 20 == 0) { MeasurePose(); if (bodySurface.Detached) failed.Add(where + ": her canvas cut off from her window after her pose was read"); }
                                // Her look at the screen copies her frame and is held while she draws on (on one PC she vanished
                                // sitting at Giant): her canvas stays her window's.
                                if (held != null)
                                {
                                    held.Dispose();
                                    held = null;
                                    if (bodySurface.Detached) failed.Add(where + ": her canvas cut off from her window while she looked at the screen");
                                }
                                if (cell % 20 == 10) { frame = bodySurface.Image; held = OwnLookNow(new Rectangle(anchor, Size)); }
                                if (!SurfaceHasHer(bodySurface)) empty.Add(where);
                            }
                        }
                }
            }
            finally
            {
                if (held != null) held.Dispose();
                SkinFolder = skinWas;
                Reskinned();
                preferences.Size = sizeWas;
                Size = canvasWas;
                bodyCells.Clear();
                facingLeft = facingWas;
                cardRefused = refusedWas;
                perchMix = mixWas;
                clip = clipWas;
                drawnClip = null;
            }
            if (failed.Count > 0) throw new Exception(failed.Count + " perch frames threw: " + string.Join(" | ", failed.GetRange(0, Math.Min(4, failed.Count)).ToArray()));
            if (empty.Count > 0) throw new Exception(empty.Count + " of " + drawn + " perch frames came out empty: " + string.Join(", ", empty.GetRange(0, Math.Min(12, empty.Count)).ToArray()));
            // On the card itself, every cell of the strips wider than one texture piece, turned a little as her breathing
            // turns her: each has her in it, so a strip in pieces reads the right piece.
            BodyGpu gpu = null;
            try { gpu = new BodyGpu(); } catch (Exception) { }
            if (gpu != null)
                using (gpu)
                using (Native.Surface drawnOn = new Native.Surface(Width, Height))
                {
                    gpu.Canvas(Width, Height);
                    foreach (Clip loop in new[] { perch, laydown })
                    {
                        Bitmap art = loop.Strip;
                        int width = art.Width / loop.Count;
                        float tall = preferences.Size * loop.Height, wide = tall * width / art.Height;
                        RectangleF box = new RectangleF(-wide / 2f + loop.ShiftX * preferences.Size, -tall / 2f + loop.ShiftY * preferences.Size, wide, tall);
                        for (int cell = 0; cell < loop.Count; cell++)
                        {
                            gpu.Clear();
                            gpu.Cell(art, cell, width, box, false, 0.6f, 0.4f, 1);
                            gpu.ReadInto(drawnOn.Pixels, Width * 4);
                            onCardCount++;
                            if (!SurfaceHasHer(drawnOn)) empty.Add((loop == perch ? "perch" : "lying") + " on the card itself, cell " + cell);
                        }
                    }
                    if (empty.Count > 0) throw new Exception(empty.Count + " frames drawn on the card itself came out empty: " + string.Join(", ", empty.GetRange(0, Math.Min(12, empty.Count)).ToArray()));
                }
            checks.Add("PASS every perch and lying frame has her in it, tweened or not, on the card and her CPU (" + drawn + " frames, and " + onCardCount + " drawn on the card itself" + (looks.Count > 1 ? ", her art and " + Path.GetFileName(looks[1]) : "") + ")");
        }

        // Her perch art as her app loads it, both ways round, the flipped set too, which only loads while she sits facing
        // left: every cell has her in it.
        private void SmokePerchArt(List<string> checks)
        {
            List<string> empty = new List<string>();
            int cells = 0;
            foreach (Clip loop in new[] { perch, perchTalk, perchBlink, perchBlinkGlitch, perchGlitch, perchDance, perchArrive })
                foreach (bool left in new[] { false, true })
                {
                    string name = loop.ArtName(left);
                    using (Bitmap art = LoadArt(name))
                    {
                        if (art == null) { empty.Add(name + " missing"); continue; }
                        int width = art.Width / loop.Count;
                        int[] pixels = new int[width * art.Height];
                        for (int cell = 0; cell < loop.Count; cell++)
                        {
                            cells++;
                            Pixels(art, new Rectangle(cell * width, 0, width, art.Height), pixels, false);
                            int solid = 0;
                            foreach (int pixel in pixels) if (((pixel >> 24) & 255) > 64) solid++;
                            if (solid < 100) empty.Add(name + " cell " + cell + " (" + solid + " solid)");
                        }
                    }
                }
            if (empty.Count > 0) throw new Exception(empty.Count + " perch cells came in empty: " + string.Join(", ", empty.GetRange(0, Math.Min(12, empty.Count)).ToArray()));
            checks.Add("PASS her perch art loads with her in every cell, both ways round (" + cells + " cells)");
        }

        // Facing left, her first frame of a clip whose left art has rested is her artist's left art, not a mirror of the
        // right.
        private void SmokeLeftArt(List<string> checks)
        {
            bool facingWas = facingLeft;
            try
            {
                Clip.RestAll(unchecked(Environment.TickCount + 100000000), 0);
                if (perch.Ready(true)) throw new Exception("Her perch's left art didn't rest, so the check can't start from it out.");
                facingLeft = true;
                Bitmap drawn = Art(perch);
                if (!perch.Ready(true) || drawn != perch.Flipped) throw new Exception("Facing left with her perch's left art rested, her first frame drew " + (drawn == perch.Strip ? "her right art mirrored" : "something else") + ".");
            }
            finally { facingLeft = facingWas; }
            checks.Add("PASS facing left, her first frame of a clip whose left art had rested is her artist's left art, loaded then, not her right art mirrored");
        }

        // Her CPU-drawn cell has nothing of the cell beside it at its edge.
        private void SmokeCellEdge(List<string> checks)
        {
            // Two cells: the first clear but for a dot in its middle, the second solid. Drawn at a third of its size, the
            // first must keep the second's colour off its right edge.
            const int wide = 60, high = 90;
            using (Bitmap strip = new Bitmap(wide * 2, high, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            using (Native.Surface surface = new Native.Surface(80, 80))
            {
                using (Graphics g = Graphics.FromImage(strip))
                {
                    g.Clear(Color.Transparent);
                    using (Brush dot = new SolidBrush(Color.FromArgb(255, 0, 200, 0))) g.FillRectangle(dot, wide / 2 - 6, high / 2 - 6, 12, 12);
                    using (Brush next = new SolidBrush(Color.FromArgb(255, 255, 0, 0))) g.FillRectangle(next, wide, 0, wide, high);
                }
                surface.ClearBody();
                bodySampler.Copy(surface, strip, 0, wide, new RectangleF(-10, -15, 20, 30), new PointF(40, 40), 0, 0, false);
                int red = 0;
                for (int y = 0; y < 80; y++)
                    for (int x = 0; x < 80; x++)
                    {
                        Color one = surface.Image.GetPixel(x, y);
                        if (one.A > 8 && one.R > one.G + 40) red++;
                    }
                if (red > 0) throw new Exception("Her CPU-drawn cell carried " + red + " pixels of the cell beside it at its edge.");
            }
            checks.Add("PASS her CPU-drawn cell, drawn at a third of its size, has none of the next cell at its edge");
        }
    }
#endif
}
